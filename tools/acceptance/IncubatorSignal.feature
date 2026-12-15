# IncubatorSignal: the Incubator gets an automation output, green while its egg is due a lullaby (or while it waits
# for an egg delivery), red otherwise. Without the feature the Incubator has no output.
#
# Needs a restart to turn on, and turned off in game the output keeps sending: the control run is n/a.
@option:IncubatorSignal
Feature: Incubator lullaby signal

  Scenario: The Incubator's output is green while its egg wants a lullaby
    Given a lab
    And a finished Incubator in the lab
    And the Incubator holds a Hatch Egg
    When 5 seconds of game time pass
    Then the Incubator's lullaby output is green
