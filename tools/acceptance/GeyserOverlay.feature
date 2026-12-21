# GeyserOverlay: a Geysers overlay that shows every geyser, vent and volcano of the asteroid that is not under fog of
# war, even one buried in rock, with its kind written under it and an outline in the colour of its state (erupting,
# active, dormant). Without the feature there is no such overlay; turned off in game, its button stays until the next
# load but the overlay shows nothing.
#
# The overlay is added to the menu as a colony loads, and only with the option on then (it is off by default), so this
# scenario runs in the launch started with every option on; its control run turns the option off in game.
@option:GeyserOverlay
Feature: Geysers overlay

  @every-option-on
  Scenario: The Geysers overlay shows a buried geyser with its kind and state
    Given a lab
    And a steam geyser in the lab
    And the geyser is buried in Granite
    When the player opens the Geysers overlay
    Then the Geysers overlay labels the geyser with its kind and outlines it in the colour of its state
