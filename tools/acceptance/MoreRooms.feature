# MoreRooms: new room types the room overlay, the room details and the codex show like the game's own, each with a
# bonus. The Substation is the example: two or more batteries and no generator, 12 to 96 tiles; its batteries lose half
# as much charge over time. Without the feature such a room is a Miscellaneous Room and its batteries leak as usual.
#
# Needs a restart to turn on, so these run in the launch started with every option on. Turned off in game, every new
# room type becomes a Miscellaneous Room at once and its bonuses stop, so each scenario has its control run (the last
# one is blocked there: the lab never becomes a Substation).
@option:MoreRooms
Feature: More room types

  Background:
    Given a lab
    And two Batteries in the lab

  Scenario: Two batteries and no generator in a room of their own make a Substation
    When 10 seconds of game time pass
    Then the room overlay shows the lab as a "Substation" within 30 seconds

  Scenario: Batteries in a Substation lose half as much charge
    When 10 seconds of game time pass
    Then the Batteries in the lab lose half as much charge as other Batteries

  Scenario: Turned off, a Substation is a Miscellaneous Room again and nothing is destroyed
    Given the lab has become a "Substation"
    When the player turns the option MoreRooms off
    Then the room overlay shows the lab as a "Miscellaneous Room" within 10 seconds
    And the two Batteries are still there

  # 200 % would double the 50 %, and a battery that never leaks is too much: 75 % is the most.
  Scenario: Stronger work bonuses, set in game, reach the Batteries of a Substation
    Given the lab has become a "Substation"
    When the player sets the rooms' work bonuses to 200 %
    Then the Batteries in the lab lose 75 % less charge than other Batteries
    When the player sets the rooms' work bonuses to 50 %
    Then the Batteries in the lab lose 25 % less charge than other Batteries

  # Base game (no Spaced Out, no content pack): the same rooms are made, and the room overlay leaves out the Service Bay,
  # which needs the Bionic Booster Pack in the colony. Turned off in game, the legend leaves the new room types out.
  @base-game
  Scenario: Base game: two batteries and no generator in a room of their own make a Substation
    When 10 seconds of game time pass
    Then the room overlay shows the lab as a "Substation" within 30 seconds

  @base-game
  Scenario: Base game: the room overlay lists the new rooms but not the Service Bay of a pack the colony lacks
    Given the game has the "Service Bay" room type
    When the player opens the room overlay
    Then the room overlay's legend lists "Substation"
    And the room overlay's legend does not list "Service Bay"
