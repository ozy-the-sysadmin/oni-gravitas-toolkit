# GymSchedule: a Gym room (two or more Manual Generators, no other generator, a decoration, 12 to 64 tiles) and an
# Exercise shift on the Schedule screen; during it, Duplicants run the Gym's Manual Generators until the shift ends.
# The shift is saved as Work hours plus a list, so a save loads without the mod. Without the feature there is no Gym and
# no Exercise shift to paint.
#
# Needs a restart to turn on, so these run in the launch started with every option on. Turned off in game, the Gym is a
# Miscellaneous Room and the Exercise paint button leaves the Schedule screen, so each scenario has its control run.
# The lab is 12 cells wide: its 50 tiles fit the Gym's 64. Each generator sits on a wire of its own: a generator on no
# circuit is not operational and offers no work. The decoration is a Crown Moulding: an empty Flower Pot is not a decor
# item in the game (only a healthy decor plant in it is).
@option:GymSchedule
Feature: Gym and Exercise shifts

  Background:
    Given a lab of 12 by 7 cells
    And two wired Manual Generators and a Crown Moulding in the lab

  Scenario: Manual Generators and a decoration in a room of their own make a Gym
    When 10 seconds of game time pass
    Then the room overlay shows the lab as a "Gym" within 30 seconds

  Scenario: A Duplicant on an Exercise shift runs the Gym's Manual Generators
    Given a Duplicant in the lab
    And the Duplicant has a schedule of its own
    And the lab has become a "Gym"
    When the player paints the Duplicant's whole schedule with Exercise
    Then the Duplicant exercises on a Manual Generator within 3 minutes

  Scenario: The Exercise shift is kept through save and load
    Given a Duplicant in the lab
    And the Duplicant has a schedule of its own
    When the player paints the Duplicant's whole schedule with Exercise
    And the colony is saved and loaded again
    Then the Duplicant's schedule is Exercise all day

  Scenario: With 200 % extra experience, a Gym trains Athletics three times as fast
    Given a Duplicant in the lab
    And the Duplicant has a schedule of its own
    And the lab has become a "Gym"
    And a Gym gives 200 % extra Athletics experience
    When the player paints the Duplicant's whole schedule with Exercise
    Then the Duplicant exercises on a Manual Generator within 3 minutes
    And running the generator trains Athletics 3 times as fast as elsewhere

  Scenario: With no extra experience, a Gym's generators show no bonus
    Given the lab has become a "Gym"
    Then the Manual Generators show the Gym's bonus
    When the player sets a Gym's extra Athletics experience to 0 %
    Then the Manual Generators show no Gym bonus
