# PipedSodaFountain: the Soda Fountain gets a gas pipe input (top left, beside its water input); while a built pipe
# ends there, it takes its Carbon Dioxide from the pipe and Duplicants stop carrying Carbon Dioxide to it. Without the
# feature it has no gas input: Duplicants always carry its Carbon Dioxide by hand.
#
# Needs a restart to turn on, so these run in the launch started with every option on. The port is part of the
# building, made at start-up: turned off in game, nothing changes until a restart, so the first two scenarios have no
# control run (n/a); the last scenario checks the restart with the option off instead. The @option
# tags sit on the scenarios: the last one runs with every option off.
Feature: Piped Soda Fountain

  @option:PipedSodaFountain
  Scenario: The Soda Fountain takes its Carbon Dioxide by pipe
    Given a lab
    And a finished Soda Fountain in the lab
    And the Soda Fountain has power
    And a Liquid Pipe ends at the Soda Fountain's input
    And Water flows in the Liquid Pipe
    And a Gas Pipe ends at the Soda Fountain's input
    And Carbon Dioxide flows in the Gas Pipe
    When 2 seconds of game time pass
    Then the Soda Fountain fills with Carbon Dioxide within 60 seconds

  @option:PipedSodaFountain
  Scenario: A piped Soda Fountain keeps its pipe through save and load
    Given a lab
    And a finished Soda Fountain in the lab
    And a Gas Pipe ends at the Soda Fountain's input
    When the colony is saved as "PipedSodaFountain" and loaded again
    Then the Soda Fountain and the Gas Pipe on it are still there
    And Duplicants stop carrying Carbon Dioxide to the Soda Fountain within 10 seconds

  @every-option-off @save:PipedSodaFountain.sav
  Scenario: Turned off, the port leaves existing Soda Fountains and nothing is destroyed
    When 10 seconds of game time pass
    Then the Soda Fountain and the Gas Pipe on it are still there
    And Duplicants carry Carbon Dioxide to the Soda Fountain by hand again
