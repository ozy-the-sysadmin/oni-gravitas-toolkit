# SweepyDockPorts: Sweepy's Dock gets a conveyor output and a liquid output (top row); with a rail or pipe on a port,
# what Sweepy swept or mopped leaves the dock by it, one packet per tick, while the dock has power. Without the
# feature the dock keeps it until Duplicants carry it away.
#
# Needs a restart to turn on, so these run in the launch started with every option on; turned off in game the ports
# stop at once, so the control runs mean something. The last scenario loads a dock saved with a rail on it, with every
# option off from the start. The @option tags sit on the scenarios for that reason. No Sweepy is needed: the dock is
# given what Sweepy would have unloaded.
Feature: Sweepy's Dock ports

  @option:SweepyDockPorts
  Scenario: What Sweepy swept leaves the dock by conveyor rail
    Given a lab
    And a finished Sweepy's Dock in the lab
    And the Sweepy's Dock has power
    And Sweepy has unloaded 50 kg of Sandstone into its dock
    And sandbox mode is on with Instant Build
    When the player builds a Conveyor Rail to the Sweepy's Dock's output
    Then the Conveyor Rail carries Sandstone within 30 seconds

  @option:SweepyDockPorts
  Scenario: What Sweepy mopped leaves the dock by pipe
    Given a lab
    And a finished Sweepy's Dock in the lab
    And the Sweepy's Dock has power
    And Sweepy has unloaded 50 kg of Water into its dock
    And sandbox mode is on with Instant Build
    When the player builds a Liquid Pipe to the Sweepy's Dock's output
    Then the Liquid Pipe carries Water within 30 seconds

  @option:SweepyDockPorts
  Scenario: A dock with a rail keeps sending by it after save and load
    Given a lab
    And a finished Sweepy's Dock in the lab
    And the Sweepy's Dock has power
    And Sweepy has unloaded 50 kg of Sandstone into its dock
    And a Conveyor Rail ends at the Sweepy's Dock's output
    When the colony is saved as "SweepyDockPorts" and loaded again
    Then the Sweepy's Dock and the Conveyor Rail on it are still there
    And the Conveyor Rail carries Sandstone within 30 seconds

  @every-option-off @save:SweepyDockPorts.sav
  Scenario: Turned off, the ports leave existing docks and nothing is destroyed
    When 10 seconds of game time pass
    Then the Sweepy's Dock and the Conveyor Rail on it are still there
