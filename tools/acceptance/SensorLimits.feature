# SensorLimits: a threshold typed into a sensor's number field may exceed the game's maximum (up to that maximum times
# the "Sensor threshold multiplier", 100 by default). Without the feature, the game clamps a typed value to its maximum
# (100000 germs for the Germ Sensor).
@option:SensorLimits
Feature: Higher sensor thresholds

  Scenario: A sensor accepts a typed threshold above the game's maximum
    Given a lab
    And a finished Germ Sensor in the lab
    When the player types 500000 as the Germ Sensor's threshold
    Then the Germ Sensor's threshold is 500000
