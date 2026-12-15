# NoManualDelivery: buildings Duplicants supply by hand get an "Allow Manual Deliveries" box; unticked, only
# Auto-Sweepers bring them their materials. Without the feature these buildings have no such box and Duplicants always
# deliver to them.
#
# Needs a restart to turn on, so these run in the launch started with every option on. Turned off in game, the box is
# hidden and every unticked building is ticked again, so the control runs mean something. The Algae Terrarium is the
# example: supplied by hand, and it works without power.
@option:NoManualDelivery
Feature: Automation-only deliveries

  Scenario: A hand-supplied building has an Allow Manual Deliveries box
    Given a lab
    And a finished Algae Terrarium in the lab
    When the player opens the details of the Algae Terrarium
    Then the Algae Terrarium offers an Allow Manual Deliveries box

  Scenario: Unticked, Duplicants stop delivering to it by hand
    Given a lab
    And a finished Algae Terrarium in the lab
    And 100 kg of loose Algae in the lab
    And a Duplicant in the lab
    When the player unticks Allow Manual Deliveries on the Algae Terrarium
    Then no Duplicant brings Algae to the Algae Terrarium within 90 seconds

  Scenario: The unticked box is kept through save and load
    Given a lab
    And a finished Algae Terrarium in the lab
    And the Algae Terrarium's Allow Manual Deliveries box is unticked
    When the colony is saved and loaded again
    Then the Algae Terrarium's Allow Manual Deliveries box is still unticked
