# GeyserOverlay: a Geysers overlay that shows every geyser, vent and volcano of the asteroid that is not under fog of
# war, even one buried in rock, with its kind written under it and an outline in the colour of its state (erupting,
# active, dormant). Without the feature there is no such overlay. Turned on in game (it is off by default), the overlay
# joins the menu at once; turned off, its button goes.
@option:GeyserOverlay
Feature: Geysers overlay

  Scenario: The Geysers overlay shows a buried geyser with its kind and state
    Given a lab
    And a steam geyser in the lab
    And the geyser is buried in Granite
    When the player opens the Geysers overlay
    Then the Geysers overlay labels the geyser with its kind and outlines it in the colour of its state

  Scenario: With names off, the Geysers overlay still outlines the geyser
    Given a lab
    And a steam geyser in the lab
    And the Geysers overlay is set to write no names
    When the player opens the Geysers overlay
    Then the Geysers overlay outlines the geyser and writes no name

  Scenario: The name size setting enlarges the names on show
    Given a lab
    And a steam geyser in the lab
    When the player opens the Geysers overlay
    And the player sets the geyser overlay's label size to 200 %
    Then the geyser overlay's labels are 200 % as large as before
