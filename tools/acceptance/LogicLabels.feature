# LogicLabels: in the automation overlay, each sensor's or gate's setting is written on the building. Without the
# feature, the overlay shows only the ports and wires.
@option:LogicLabels
Feature: Settings in the automation overlay

  Scenario: The automation overlay writes a sensor's setting on it
    Given a lab
    And a finished Germ Sensor in the lab
    When the player opens the automation overlay over the lab
    Then the automation overlay writes the Germ Sensor's threshold on it
