# PreferBreathingStations: a Duplicant short of breath in a liquid goes to a Breathing Station even if open air is a
# little closer, and takes there only the oxygen its lungs need. Without the feature the closest air wins, each use
# takes 10 kg, and a station under 10 kg does not work.
# The pool is 3 cells deep, with a ladder to the air near its left end; the station gets no more oxygen than it is given.
@option:PreferBreathingStations
Feature: Breathing Stations first

  Background:
    Given a lab of 26 by 8 cells
    And a Duplicant stands 7 cells along the lab floor

  Scenario: A Duplicant short of breath goes to the station though the open air is closer
    Given a Breathing Station with 30 kg of Oxygen 15 cells along the lab floor
    And the lab is flooded 3 cells deep, with a ladder to the air 4 cells along the floor
    When the Duplicant is down to half its breath
    Then the Duplicant catches its breath at the Breathing Station within 60 seconds

  Scenario: A use takes only the oxygen the lungs need
    Given a Breathing Station with 30 kg of Oxygen 8 cells along the lab floor
    And the lab is flooded 3 cells deep, with a ladder to the air 23 cells along the floor
    When the Duplicant is down to half its breath
    Then the Duplicant catches its breath at the Breathing Station within 60 seconds
    And the Breathing Station has more than 22 kg of Oxygen left

  Scenario: A station with 5 kg still works
    Given a Breathing Station with 5 kg of Oxygen 8 cells along the lab floor
    And the lab is flooded 3 cells deep, with a ladder to the air 23 cells along the floor
    When the Duplicant is down to half its breath
    Then the Duplicant catches its breath at the Breathing Station within 60 seconds

  Scenario: A station the player unticked stays unticked through save and load
    Given a Breathing Station with 30 kg of Oxygen 15 cells along the lab floor
    When the player unticks "Preferred over open air" on the Breathing Station
    And the colony is saved and loaded again
    Then the Breathing Station has "Preferred over open air" unticked
