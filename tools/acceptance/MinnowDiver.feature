# MinnowDiver: Minnow, the Duplicant of the Aquatic Planet's story, joins knowing Divemaster and gets breath back in
# water without using oxygen. Without the feature Minnow knows Basic Swimming only and loses breath under water. In an
# airtight suit the water does not touch Minnow, who then breathes the suit's air like everyone.
@option:MinnowDiver
Feature: Minnow the diver

  Background:
    Given a lab

  Scenario: Minnow knows Divemaster on arrival
    Given Minnow has joined the colony in the lab
    Then the Duplicant has learned "Divemaster"

  Scenario: Minnow gets breath back under water
    Given Minnow has joined the colony in the lab
    And the lab is flooded to the ceiling
    When the Duplicant is down to half its breath
    Then the Duplicant gets 40 of its breath back under water within 60 seconds

  @no-control
  Scenario: In an Atmo Suit Minnow uses the suit's oxygen, even under water
    Given Minnow has joined the colony in the lab
    And the Duplicant wears an Atmo Suit with 20 kg of Oxygen
    And the lab is flooded to the ceiling
    When 30 seconds of game time pass
    Then the Atmo Suit holds less Oxygen than before
