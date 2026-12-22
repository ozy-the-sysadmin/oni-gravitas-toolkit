# ExpandedStarmap (Spaced Out): one switch over the space family. With it on (after a restart), New colony's Space sheet
# puts a star on the starmap's centre hex, places the asteroids by their distance to it and adds wormholes, derelicts,
# anomalies and schematics; in game the sun's colony gets eclipses and flares, comets, solar panels that follow the light
# and rockets that go through wormholes. Without the switch, or without the setting a scenario tags, the game has none of
# it: no Space sheet, no sun, no eclipse, no comet, the rocket stays in the wormhole's hex, the panel makes 60 W, no signal
# or event at a derelict, and the schematic's building still needs research.
#
# ExpandedStarmap and SpaceSchematics need a restart to turn on, so these run in the launch started with every option on;
# each scenario tags the switch and the settings it goes through (a setting alone would run without the switch). Their
# control runs turn those off in game.
#
# Every scenario but the first runs on AcceptanceStarmap.sav, a colony made with the Space sheet (yellow sun, eclipses and
# flares from the start, two wormhole pairs, normal discoveries): the base save's starting asteroid stands on the centre
# hex the sun takes, and each asteroid's light is written when the world is made, so no step can add a sun to it. How to
# make that save: documentation/acceptance-plan.md, "Base saves". Rockets are built and launched with Instant Build on the
# starting asteroid and removed after; scenarios that leave notices, fog or a crew behind have the save loaded again.
Feature: Expanded starmap

  Rule: On (after a restart) and with Spaced Out, New colony has a Space sheet

    @option:ExpandedStarmap @option:ClusterSetup @option:SpaceSun
    Scenario: New colony's Space button opens the Space sheet
      Given the player is at the main menu
      And the game's default cluster is chosen for a new game
      When the player opens the New colony window
      And the player clicks the Space button in the New colony window
      Then the New colony window's Space sheet is open

  Rule: A colony made with a star has it on the centre hex; asteroids take their light from their distance

    @option:ExpandedStarmap @option:SpaceSun @save:AcceptanceStarmap.sav
    Scenario: The starmap shows the sun on its centre hex
      When the player opens the starmap
      Then the starmap shows the sun on its centre hex

    @option:ExpandedStarmap @option:SpaceSun @save:AcceptanceStarmap.sav
    Scenario: Each planetoid's starmap label shows its light, more of it nearer the sun
      Given the whole starmap is revealed
      When the player opens the starmap
      Then every planetoid's label on the starmap shows its light and radiation
      And planetoids nearer the sun have more light

    @option:ExpandedStarmap @option:SpaceSun @save:AcceptanceStarmap.sav
    Scenario: The sun is kept through save and load
      When the colony is saved and loaded again
      Then the sun stands on the starmap's centre hex

  Rule: An eclipse stops sunlight on its planetoid while it lasts

    @option:ExpandedStarmap @option:SpaceSun @option:SkyEvents @save:AcceptanceStarmap.sav @timeout:1500
    Scenario: An eclipse leaves the colony's asteroid without sunlight
      Given an eclipse of the colony's asteroid is due within a cycle
      When the time of the eclipse comes
      Then the colony's asteroid gets no sunlight
      And a notice says an eclipse began on the colony's asteroid

    @option:ExpandedStarmap @option:SpaceSun @option:SkyEvents @save:AcceptanceStarmap.sav @timeout:1500
    Scenario: Turning the Eclipses setting off ends an eclipse
      Given an eclipse of the colony's asteroid is due within a cycle
      When the time of the eclipse comes
      Then the colony's asteroid gets no sunlight
      When the player turns the Eclipses setting off
      Then the colony's asteroid gets sunlight again

    @option:ExpandedStarmap @option:SpaceSun @option:SkyEvents @save:AcceptanceStarmap.sav @timeout:1500
    Scenario: With the eclipse and flare notices off, an eclipse comes without a notice
      Given an eclipse of the colony's asteroid is due within a cycle
      And the eclipse and flare notices are turned off
      When the time of the eclipse comes
      Then the colony's asteroid gets no sunlight
      And no notice says an eclipse began on the colony's asteroid

  Rule: A solar flare raises light and radiation on its asteroid while it lasts

    @option:ExpandedStarmap @option:SpaceSun @option:SkyEvents @save:AcceptanceStarmap.sav @timeout:1500
    Scenario: Turning the Solar flares setting off ends a flare
      Given a solar flare on the colony's asteroid is due within a cycle
      When the time of the solar flare comes
      Then the colony's asteroid gets more radiation than its own
      When the player turns the Solar flares setting off
      Then the colony's asteroid gets only its own radiation

  Rule: A comet stops on a free outer hex, with a notice ahead

    @option:ExpandedStarmap @option:SpaceSun @option:SpaceComet @save:AcceptanceStarmap.sav
    Scenario: A comet is announced before it comes
      Given the next comet is due in 300 seconds
      When 10 seconds of game time pass
      Then a notice says a comet is coming

    @option:ExpandedStarmap @option:SpaceSun @option:SpaceComet @save:AcceptanceStarmap.sav
    Scenario: A comet stops on a free hex of the outer starmap
      Given the next comet is due in 20 seconds
      When 40 seconds of game time pass
      Then a comet is on a free hex of the outer starmap
      And a notice says a comet arrived

    @option:ExpandedStarmap @option:SpaceSun @option:SpaceComet @save:AcceptanceStarmap.sav
    Scenario: With the time between comets set to Rare, the next one is 120 to 200 cycles away
      Given the time between comets is set to "Rare"
      And the next comet is due in 20 seconds
      When 40 seconds of game time pass
      Then the comet after this one comes 120 to 200 cycles later

    @option:ExpandedStarmap @option:SpaceSun @option:SpaceComet @save:AcceptanceStarmap.sav
    Scenario: A comet set to stay Long leaves after 20 to 30 cycles
      Given how long a comet stays is set to "Long"
      And the next comet is due in 20 seconds
      When 40 seconds of game time pass
      Then the comet leaves 20 to 30 cycles after it came

  Rule: A rocket flying into a wormhole comes out at its white hole

    @option:ExpandedStarmap @option:Wormholes @save:AcceptanceStarmap.sav @fresh
    Scenario: A rocket that reaches a wormhole comes out at its white hole
      Given a rocket in space
      And the rocket has just reached a wormhole it was sent to
      When 5 seconds of game time pass
      Then the rocket is at the wormhole's white hole
      And a notice says the rocket came out of a white hole

  Rule: A rocket's solar panel in flight makes more power near the sun

    @option:ExpandedStarmap @option:SpaceSun @option:RocketSolarDistance @save:AcceptanceStarmap.sav @fresh
    Scenario: Beside the sun, a rocket's Solar Panel Module makes more than the game's 60 W
      Given a rocket with a Solar Panel Module in space
      And the rocket is stopped beside the sun
      When 10 seconds of game time pass
      Then the rocket's Solar Panel Module makes more than 60 W within 20 seconds

    @option:ExpandedStarmap @option:SpaceSun @option:RocketSolarDistance @save:AcceptanceStarmap.sav @fresh
    Scenario: With the least set to 50 %, a rocket's Solar Panel Module makes 30 W at the edge of the starmap
      Given a rocket with a Solar Panel Module in space
      And the least rocket solar power is set to 50 %
      And the rocket is stopped at the edge of the starmap
      When 10 seconds of game time pass
      Then the rocket's Solar Panel Module makes about 30 W within 20 seconds

  Rule: A revealed derelict shows an unknown signal; a crewed rocket that explores it gets its reward

    @option:ExpandedStarmap @option:SpaceDiscoveries @save:AcceptanceStarmap.sav
    Scenario: A derelict whose hex is revealed shows an unknown signal
      Given a derelict on a hidden hex of the starmap
      When a telescope reveals the derelict's hex
      Then the starmap shows an unknown signal at the derelict's hex
      And a notice says an unknown signal was found

    @option:ExpandedStarmap @option:SpaceDiscoveries @save:AcceptanceStarmap.sav @fresh
    Scenario: Exploring a derelict leaves its reward in the hex
      Given a lab
      And a Duplicant in the lab
      And the Duplicant is aboard a rocket in space
      And the rocket is stopped at a derelict whose task is done
      When the player opens the derelict's event and opens the hatch
      Then the derelict's reward waits in its hex for a cargo bay
      And the derelict is marked explored on the starmap

  Rule: A claimed schematic adds its building to the build menu without research

    @option:ExpandedStarmap @option:SpaceDiscoveries @option:SpaceSchematics @save:AcceptanceStarmap.sav @fresh
    Scenario: The schematic found in a derelict unlocks its building
      Given a lab
      And a Duplicant in the lab
      And the Duplicant is aboard a rocket in space
      And the rocket is stopped at a derelict holding a schematic, its task done
      When the player opens the derelict's event and opens the hatch
      Then the schematic's building can be chosen in the build menu without research
