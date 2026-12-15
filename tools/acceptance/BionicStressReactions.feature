# BionicStressReactions (Bionic Booster Pack): new Bionic Duplicants get a random stress reaction (Stunner, Destructive or
# Vomiter) and Overjoyed response; a Bionic's vomit is gunk taken from its own gunk tank. Without the feature every new
# Bionic is a Stunner, and a Bionic's vomit is gunk made from nothing (its tank keeps what it holds).
@option:BionicStressReactions
Feature: Bionic stress and joy reactions

  Scenario: New Bionic Duplicants roll the added stress reactions
    When the player looks through 30 Bionic Duplicant offers at the Printing Pod
    Then some of the Bionic offers are Destructive or Vomiters under stress

  Scenario: A Bionic's vomit is gunk from its own tank
    Given a lab
    And a Bionic Duplicant in the lab
    And the Duplicant's gunk tank holds 20 kg
    When the Duplicant throws up
    Then the Duplicant's gunk tank gives about 0.9 kg to its vomit within 2 minutes
