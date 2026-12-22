# SteamDeck: controller play shaped for the Steam Deck. With "Deck mode on this PC" (SteamDeckOnPc) a PC is served as a
# Deck: a compact interface replaces the game's HUD parts, held buttons open wheels (Y builds, X tools, the overlays
# button overlays), a tap is still the game's press, View held speeds the game up, B closes the game's message window, A
# held on a switch flips it (with Instant switch toggle), no wheel opens over the pause menu, and the pause menu has a
# "Deck controls" page. Without the feature every press is the game's own and the game's HUD stays.
# The harness has no Steam Input: the steps make the gamepad controller the game would and press buttons through
# KInputController.QueueControllerEvent (Klei's layout: the overlays button is R4; the mod's own layout puts it on R2,
# which only Steam Input can give).
# For the player: everything by controller and touch on a real Deck (the mod's layout, R2 and L2, the trackpad and
# the sticks, haptics, touch on the corner buttons and the wheels, the interface's looks at the Deck's size).
@option:SteamDeck
Feature: Steam Deck

  Scenario: Deck mode on a PC replaces the game's HUD parts with the compact interface
    When the player turns on Deck mode for this PC
    Then the compact Deck interface is up
    And the game's build menu, overlay menu and management menu are shrunk away but still running

  # Sandbox's Instant Build makes every building placeable: the colony's loose materials do not decide what is in hand.
  Scenario: Holding Y opens the Build wheel, and a building picked from it is in hand
    Given sandbox mode is on with Instant Build
    And Deck mode is on for this PC
    And the player plays with a controller
    When the player holds Y on the controller
    Then the Deck's Build wheel is open
    When the player presses up on the D-pad
    And the player taps A on the controller
    And the player taps A on the controller
    Then a building from the Build wheel is in hand
    And no Deck wheel is open

  Scenario: Holding X opens the Tools wheel instead of the Dig tool
    Given Deck mode is on for this PC
    And the player plays with a controller
    When the player holds X on the controller
    Then the Deck's Tools wheel is open
    And the game's Dig tool is not in hand

  Scenario: Holding the overlays button opens the overlays wheel
    Given Deck mode is on for this PC
    And the player plays with a controller
    When the player holds R4 on the controller
    Then the Deck's Overlays wheel is open
    And no overlay is on yet

  Scenario: A tap of X is still the game's Dig tool, a hold opens the Tools wheel
    Given Deck mode is on for this PC
    And the player plays with a controller
    When the player taps X on the controller
    Then the Dig tool is in hand
    And no Deck wheel is open
    When the player taps B on the controller
    And the player holds X on the controller
    Then the Deck's Tools wheel is open

  Scenario: With letting go picks, releasing the button picks the slot aimed at
    Given the "Steam Deck: letting go picks" setting is on
    And Deck mode is on for this PC
    And the player plays with a controller
    When the player holds X on the controller, aims at the top slot and lets go
    Then no Deck wheel is open
    And a tool picked from the Deck's wheel is in hand

  Scenario: With letting go picks, releasing the button with nothing aimed leaves the wheel open
    Given the "Steam Deck: letting go picks" setting is on
    And Deck mode is on for this PC
    And the player plays with a controller
    When the player holds X on the controller
    Then the Deck's Tools wheel is open

  # Without the feature the press is the Dig tool too: no control run.
  @no-control
  Scenario: A longer hold time makes the same press a tap
    Given a press on the controller is a hold after 0.6 seconds
    And Deck mode is on for this PC
    And the player plays with a controller
    When the player presses X on the controller for 0.35 seconds
    Then the Dig tool is in hand
    And no Deck wheel is open

  Scenario: The column lists as many alerts as the player asks for
    Given the Deck's column shows 2 alerts
    And 5 different alerts are raised in the colony
    When the player turns on Deck mode for this PC
    Then the Deck's column lists 2 alerts and how many more there are

  Scenario: The column can stay large
    Given the "Steam Deck: always large column" setting is on
    When the player turns on Deck mode for this PC
    Then the Deck's column stays enlarged without a touch

  Scenario: View held speeds the game up one step at a time to 3
    Given Deck mode is on for this PC
    And the player plays with a controller
    And the game is paused at speed 1
    When the player holds View on the controller for 2 seconds
    Then the game sped up one step at a time to speed 3
    And the game still runs at speed 3 after View is let go

  Scenario: B closes the game's message window
    Given Deck mode is on for this PC
    And the player plays with a controller
    And a story message is open on screen
    When the player taps B on the controller
    Then the story message has closed

  @option:InstantSwitchToggle
  Scenario: A held on a Signal Switch flips it
    Given a lab
    And a finished Signal Switch in the lab
    And Deck mode is on for this PC
    And the player plays with a controller
    When the player keeps A pressed over the Signal Switch
    Then the Signal Switch has flipped within 5 seconds

  Scenario: No wheel opens over the pause menu
    Given Deck mode is on for this PC
    And the player plays with a controller
    When the player taps Menu on the controller
    Then the pause menu is open
    When the player holds X on the controller
    Then no Deck wheel is open
    When the player taps B on the controller
    Then the pause menu is closed
    When the player holds X on the controller
    Then the Deck's Tools wheel is open

  Scenario: The pause menu has a Deck controls page
    Given Deck mode is on for this PC
    And the player plays with a controller
    When the player taps Menu on the controller
    Then the pause menu lists the row "Deck controls"
    When the player picks "Deck controls" in the pause menu
    Then the Deck controls page is open

  Scenario: Turned off in game, the game's own HUD comes back
    Given Deck mode is on for this PC
    Then the compact Deck interface is up
    When the player turns the option SteamDeck off
    Then the game's build menu, overlay menu and management menu are back at their own size
    And the compact Deck interface is gone

  Scenario: Turned off in game, a held button is the game's own press again
    Given Deck mode is on for this PC
    And the player plays with a controller
    Then the compact Deck interface is up
    When the player turns the option SteamDeck off
    And the player holds X on the controller
    Then the Dig tool is in hand
    And no Deck wheel is open

  # Base game: one asteroid, no content pack; the compact interface's colony panel and places and the Build wheel's
  # categories are built from what this colony has.
  @base-game
  Scenario: Base game: Deck mode on a PC replaces the game's HUD parts with the compact interface
    When the player turns on Deck mode for this PC
    Then the compact Deck interface is up
    And the game's build menu, overlay menu and management menu are shrunk away but still running

  @base-game
  Scenario: Base game: holding Y opens the Build wheel, and a building picked from it is in hand
    Given sandbox mode is on with Instant Build
    And Deck mode is on for this PC
    And the player plays with a controller
    When the player holds Y on the controller
    Then the Deck's Build wheel is open
    When the player presses up on the D-pad
    And the player taps A on the controller
    And the player taps A on the controller
    Then a building from the Build wheel is in hand
    And no Deck wheel is open
