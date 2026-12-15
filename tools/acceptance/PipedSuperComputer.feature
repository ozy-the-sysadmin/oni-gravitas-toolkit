# PipedSuperComputer: the Super Computer gets a liquid pipe input (bottom left); while a built pipe ends there, it takes
# its Water from the pipe and Duplicants stop carrying Water to it. Without the feature it has no pipe input: a pipe on
# that cell does nothing and Duplicants always carry its Water by hand.
#
# Needs a restart to turn on, so these run in the launch started with every option on. The port is part of the
# building's definition, made at start-up: turned off in game, nothing changes until a restart, so the first two
# scenarios have no control run (n/a); the last scenario checks the restart with the option off instead.
# The pipe's intake itself is not checked: the Super Computer works only with a research in progress, which the base
# saves must not have. The @option tags sit on the scenarios: the last one runs with every option off.
Feature: Piped Super Computer

  @option:PipedSuperComputer
  Scenario: A pipe on its input stops the hand deliveries of Water
    Given a lab
    And a finished Super Computer in the lab
    And sandbox mode is on with Instant Build
    When the player builds a Liquid Pipe to the Super Computer's input
    Then Duplicants stop carrying Water to the Super Computer within 10 seconds

  @option:PipedSuperComputer
  Scenario: A piped Super Computer keeps its pipe through save and load
    Given a lab
    And a finished Super Computer in the lab
    And a Liquid Pipe ends at the Super Computer's input
    When the colony is saved as "PipedSuperComputer" and loaded again
    Then the Super Computer and the Liquid Pipe on it are still there
    And Duplicants stop carrying Water to the Super Computer within 10 seconds

  @every-option-off @save:PipedSuperComputer.sav
  Scenario: Turned off, the port leaves existing Super Computers and nothing is destroyed
    When 10 seconds of game time pass
    Then the Super Computer and the Liquid Pipe on it are still there
    And Duplicants carry Water to the Super Computer by hand again
