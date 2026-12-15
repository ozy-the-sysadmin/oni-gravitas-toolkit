# GermSensorFilter: a Germ Sensor lists the germ types; an unticked type reads as no germs, so the sensor reacts only to
# the types the player cares about. Without the feature the sensor counts every germ type and has no list.
@option:GermSensorFilter
Feature: Germ sensor filter

  Background:
    Given a lab
    And a finished Germ Sensor in the lab

  Scenario: An unticked germ type reads as no germs
    Given the air at the Germ Sensor carries 1000000 "Slimelung" germs
    When the player unticks "Slimelung" in the Germ Sensor's germ types
    Then the Germ Sensor reads no germs while "Slimelung" germs are at it

  Scenario: The ticks are kept through save and load
    When the player unticks "Slimelung" in the Germ Sensor's germ types
    And the colony is saved and loaded again
    Then the Germ Sensor still has "Slimelung" unticked
