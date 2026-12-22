# QueueForSinks: a Duplicant passing a wash station that is in use waits for it, when the station's queue is on (its
# Enable Queue button; new stations start with the "Queue at new stations" value). Without the feature the Duplicant
# walks past unwashed, and stations have no queue button.
@option:QueueForSinks
Feature: Queue for sinks

  Scenario: A Duplicant waits for a busy Wash Basin whose queue is on
    Given a lab
    And a finished Wash Basin in the middle of the lab
    And the Wash Basin is full of water
    And two Duplicants in the lab
    And the two Duplicants have germs on their hands
    When the player presses "Enable Queue" on the Wash Basin
    And the player sends the two Duplicants to the left end of the lab
    Then the second Duplicant washes at the Wash Basin within 30 seconds

  Scenario: A new station starts with the "Queue at new stations" value
    Given a lab
    And new wash stations start with their queue on
    And sandbox mode is on with Instant Build
    When the player builds a Wash Basin in the lab
    Then the Wash Basin offers "Disable Queue"

  Scenario: The queue setting is kept through save and load
    Given a lab
    And new wash stations start with their queue off
    And a finished Wash Basin in the lab
    When the player presses "Enable Queue" on the Wash Basin
    And the colony is saved and loaded again
    Then the Wash Basin offers "Disable Queue"

  # A wait of 20 seconds, the default, would end before the first Duplicant has washed.
  Scenario: With a longer wait, a Duplicant waits out a slow wash
    Given a lab
    And a finished Wash Basin in the middle of the lab
    And the Wash Basin is full of water
    And a wash at the Wash Basin takes 35 seconds
    And Duplicants wait up to 60 seconds at a wash station
    And two Duplicants in the lab
    And the two Duplicants have germs on their hands
    When the player presses "Enable Queue" on the Wash Basin
    And the player sends the two Duplicants to the left end of the lab
    Then the second Duplicant washes at the Wash Basin within 80 seconds
